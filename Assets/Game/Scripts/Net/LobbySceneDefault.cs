using UnityEngine;

namespace DarkFantasy.Net
{
    /// <summary>
    /// Tells the bootstrapped <see cref="LobbyState"/> which scene this one's Start button loads.
    /// It exists because LobbyState creates itself at runtime and therefore has no inspector for
    /// anyone to type a scene name into — so the scene carries the answer instead.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LobbySceneDefault : MonoBehaviour
    {
        public string sceneName = "Maze";

        void Start()
        {
            var lobby = LobbyState.Instance;
            if (lobby == null || string.IsNullOrEmpty(sceneName)) return;

            // Only while nobody has picked yet: re-entering the lobby after a round must not undo
            // the host's choice.
            if (string.IsNullOrEmpty(lobby.gameScene)) lobby.gameScene = sceneName;
        }
    }
}
