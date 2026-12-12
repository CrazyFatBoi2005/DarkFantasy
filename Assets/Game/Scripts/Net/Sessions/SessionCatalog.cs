using System;
using System.Collections.Generic;

namespace DarkFantasy.Net
{
    /// <summary>Where a room was created. Each entry point lists only its own rooms.</summary>
    public enum SessionEntryPoint
    {
        /// <summary>Main menu → PortalFloor hub → expedition.</summary>
        Hub,
        /// <summary>Frank's Farm launched on its own.</summary>
        Farm
    }

    /// <summary>One row of the room list, already reduced to what the screen shows.</summary>
    public struct SessionEntry
    {
        public string Id;
        public string Name;
        public string Host;
        public string Place;
        public int Players;
        public int MaxPlayers;
        /// <summary>The expedition has left or the host closed the room: shown, but not joinable.</summary>
        public bool Locked;
        public DateTime Created;

        public bool Joinable => !Locked && Players < MaxPlayers;
    }

    /// <summary>
    /// Pure rules for the room list: the session properties a host publishes, the server-side filter
    /// a client queries with, and the order rows are shown in. No service calls, so Edit Mode tests
    /// cover all of it.
    /// </summary>
    public static class SessionCatalog
    {
        public const int MaxPlayers = 4;
        public const int MaxRoomNameChars = 32;
        public const int QueryCount = 50;

        // Indexed properties are the only ones the Lobby service can filter on (String1..String5).
        public const string EntryKey = "entry";
        public const string VersionKey = "version";
        public const string HostKey = "host";
        public const string PlaceKey = "place";

        public const string PlaceHub = "hub";
        public const string PlaceMaze = "maze";
        public const string PlaceFarm = "farm";

        public static string EntryValue(SessionEntryPoint entry) => entry == SessionEntryPoint.Farm ? "farm" : "hub";

        /// <summary>Scene name → the place token stored in the room. Unknown scenes fall back to the entry point.</summary>
        public static string PlaceFor(string sceneName, SessionEntryPoint entry)
        {
            switch (sceneName)
            {
                case "Lobby":
                case PortalSessionFlow.HubScene: return PlaceHub;
                case "Maze": return PlaceMaze;
                case "FranksConveyor": return PlaceFarm;
                default: return entry == SessionEntryPoint.Farm ? PlaceFarm : PlaceHub;
            }
        }

        public static string PlaceLabel(string place, bool russian)
        {
            switch (place)
            {
                case PlaceMaze: return russian ? "Лабиринт" : "Maze";
                case PlaceFarm: return russian ? "Ферма" : "Farm";
                default: return russian ? "Хаб" : "Hub";
            }
        }

        /// <summary>Trims, collapses control characters and caps length; falls back to the host's name.</summary>
        public static string CleanRoomName(string roomName, string hostName)
        {
            string value = Clean(roomName);
            if (value.Length == 0)
            {
                string host = Clean(hostName);
                value = host.Length == 0 ? "Room" : host;
            }
            return value.Length <= MaxRoomNameChars ? value : value.Substring(0, MaxRoomNameChars);
        }

        static string Clean(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            var chars = value.Trim().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (char.IsControl(chars[i])) chars[i] = ' ';
            }
            return new string(chars).Trim();
        }

        /// <summary>The value a client must match to see a room; see <see cref="SessionVersion"/>.</summary>
        public static string VersionValue => SessionVersion.Current;

        /// <summary>Rows that can be joined first, then the newest; locked rooms sink to the bottom.</summary>
        public static void Sort(List<SessionEntry> entries)
        {
            entries.Sort((a, b) =>
            {
                if (a.Joinable != b.Joinable) return a.Joinable ? -1 : 1;
                int created = b.Created.CompareTo(a.Created);
                return created != 0 ? created : string.CompareOrdinal(a.Id, b.Id);
            });
        }

        /// <summary>Builds a row from the raw fields of a listed session.</summary>
        public static SessionEntry Entry(string id, string name, int maxPlayers, int availableSlots, bool locked,
            DateTime created, IReadOnlyDictionary<string, string> properties)
        {
            string host = Read(properties, HostKey);
            return new SessionEntry
            {
                Id = id ?? "",
                Name = CleanRoomName(name, host),
                Host = Clean(host),
                Place = Read(properties, PlaceKey),
                MaxPlayers = Math.Max(1, maxPlayers),
                Players = Math.Max(0, Math.Min(maxPlayers, maxPlayers - availableSlots)),
                Locked = locked,
                Created = created
            };
        }

        /// <summary>
        /// Same test the server-side list filter applies, for rooms reached by code. Rooms without
        /// the properties (created by an older build) never match.
        /// </summary>
        public static bool Matches(IReadOnlyDictionary<string, string> properties, SessionEntryPoint entry, string version) =>
            Read(properties, EntryKey) == EntryValue(entry) && Read(properties, VersionKey) == version;

        static string Read(IReadOnlyDictionary<string, string> properties, string key) =>
            properties != null && properties.TryGetValue(key, out var value) && value != null ? value : "";
    }
}
