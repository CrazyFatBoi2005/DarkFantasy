using UnityEngine;

namespace DarkFantasy.Net
{
    /// <summary>
    /// The way out. Put it on a trigger collider at the maze exit — a survivor who touches it is
    /// out of the round.
    ///
    /// The check runs on the server only. Every machine has this collider and every machine sees
    /// bodies pass through it, so letting clients report escapes would mean four reports per
    /// escape, three of them from machines whose copy of the body is an interpolated guess.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class EscapeZone : MonoBehaviour
    {
        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            var game = MazeGame.Instance;
            if (game == null || !game.IsServer) return;

            var player = other.GetComponentInParent<NetPlayer>();
            if (player != null) game.ReportEscape(player);
        }
    }
}
