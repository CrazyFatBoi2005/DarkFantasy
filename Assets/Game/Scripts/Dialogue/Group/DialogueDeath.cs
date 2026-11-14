using DarkFantasy.Skeleton;
using Unity.Netcode;

namespace DarkFantasy.Dialogue
{
    /// <summary>
    /// Bridge between the dialogue system and the player-death system. It reads the state of the player body only;
    /// there is no dependency on a <c>SkeletonWorld</c> being present, so a scene without the skeleton system simply
    /// reports every player as alive.
    /// </summary>
    public static class DialogueDeath
    {
        /// <summary>False while the body of this player is ash-dead (<see cref="SkeletonBody.AshDead"/>).</summary>
        public static bool IsAlive(NetworkObject playerObject)
        {
            if (playerObject == null) return true;
            var body = playerObject.GetComponentInChildren<SkeletonBody>(true);
            return body == null || !body.AshDead;
        }
    }
}
