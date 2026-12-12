using DarkFantasy.Net;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>
    /// One room in the online list. Lives on the shared Sessions/SessionRow prefab, a TerminalButton
    /// variant: the room name is the button's own Label, so focus and selection tint it exactly like
    /// every other menu entry, while host, players, place and state stay in calmer secondary ink.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class UiSessionRow : MonoBehaviour
    {
        [SerializeField] private Text roomName;
        [SerializeField] private Text host;
        [SerializeField] private Text players;
        [SerializeField] private Text place;
        [SerializeField] private Text state;

        public Button Button => GetComponent<Button>();

        public void Bind(SessionEntry entry, bool russian)
        {
            // Names come from other players: never let them carry markup.
            roomName.supportRichText = host.supportRichText = false;
            roomName.text = entry.Name;
            host.text = entry.Host;
            players.text = entry.Players + "/" + entry.MaxPlayers;
            place.text = SessionCatalog.PlaceLabel(entry.Place, russian);
            state.text = StateLabel(entry, russian);
            Button.interactable = entry.Joinable;
        }

        public static string StateLabel(SessionEntry entry, bool russian)
        {
            if (entry.Locked) return russian ? "ЗАКРЫТА" : "CLOSED";
            if (entry.Players >= entry.MaxPlayers) return russian ? "ПОЛНАЯ" : "FULL";
            return "";
        }
    }
}
