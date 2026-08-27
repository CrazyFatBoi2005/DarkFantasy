using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Net
{
    /// <summary>
    /// In-round status panel and the host's start button. IMGUI for the same reason
    /// <see cref="LobbyHud"/> is: this is scaffolding for a playtest, and a canvas prefab would be
    /// one more thing to keep in three scenes.
    ///
    /// Bootstraps itself next to <see cref="LobbyState"/>, so no scene has to remember it.
    /// Draws nothing outside a live session.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoundHud : MonoBehaviour
    {
        const float DesignHeight = 900f;
        const float Width = 300f;

        bool visible = true;

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f3Key.wasPressedThisFrame) visible = !visible;
        }

        void OnGUI()
        {
            if (!visible) return;

            var game = MazeGame.Instance;
            if (game == null || !game.IsSpawned) return;

            float scale = Mathf.Max(1f, Screen.height / DesignHeight);
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            // Top-right, so it never fights the lobby panel in the top-left corner.
            float x = Screen.width / scale - Width - 12f;
            GUILayout.BeginArea(new Rect(x, 12f, Width, 220f), GUI.skin.box);

            var me = NetPlayer.Local;
            if (me != null)
            {
                GUILayout.Label(me.IsMonster
                    ? "YOU ARE THE MONSTER — hunt them down"
                    : me.Escaped ? "ESCAPED" : me.Caught ? "CAUGHT" : "RUN — find the way out");
            }

            MazeGame.Counts(out int running, out int escaped, out int caught);
            GUILayout.Label($"running {running}   escaped {escaped}   caught {caught}");

            switch (game.Phase)
            {
                case RoundPhase.Running:
                    if (game.HoldLeft > 0f) GUILayout.Label($"monster held: {game.HoldLeft:F0}s");
                    if (game.TimeLeft > 0f) GUILayout.Label($"time: {game.TimeLeft:F0}s");
                    break;
                case RoundPhase.MonsterWon:
                    GUILayout.Label("ROUND OVER — the monster won");
                    break;
                case RoundPhase.SurvivorsWon:
                    GUILayout.Label("ROUND OVER — survivors escaped");
                    break;
                default:
                    GUILayout.Label("waiting for the host to start");
                    break;
            }

            if (game.IsServer)
            {
                GUILayout.Space(6f);
                if (GUILayout.Button(game.Phase == RoundPhase.Running ? "Restart round" : "Start round"))
                {
                    game.StartRound();
                }
            }

            GUILayout.EndArea();
            GUI.matrix = previous;
        }
    }
}
