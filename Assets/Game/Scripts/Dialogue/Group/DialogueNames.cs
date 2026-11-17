using DarkFantasy.Net;

namespace DarkFantasy.Dialogue
{
    public static class DialogueNames
    {
        /// <summary>Lobby name when known, otherwise a stable "Player N". Names are resolved on the server and sent in snapshots.</summary>
        public static string Of(ulong clientId)
        {
            var lobby = LobbyState.Instance;
            if (lobby != null)
                for (int i = 0; i < lobby.Members.Count; i++)
                    if (lobby.Members[i].ClientId == clientId && !string.IsNullOrWhiteSpace(lobby.Members[i].Name)) return lobby.Members[i].Name;
            return "Player " + (clientId + 1);
        }
    }
}
