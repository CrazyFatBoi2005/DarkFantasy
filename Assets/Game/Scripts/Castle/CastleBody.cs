using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Reads the real systems of a player body. The castle never fakes a system: when a player body has no skeleton
    /// system the corresponding obstacle reports "not available" and the controller skips it (and says so).
    /// </summary>
    public static class CastleBody
    {
        private static SkeletonWorld cachedWorld;
        private static float nextLookup;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { cachedWorld = null; nextLookup = 0f; }

        /// <summary>The scene's skeleton authority, or null (the hub has none until its player body has a skeleton).</summary>
        public static SkeletonWorld World
        {
            get
            {
                if (cachedWorld != null) return cachedWorld;
                if (Time.unscaledTime < nextLookup) return null;
                nextLookup = Time.unscaledTime + 1f;
                cachedWorld = Object.FindFirstObjectByType<SkeletonWorld>();
                return cachedWorld;
            }
        }

        public static NetworkObject PlayerOf(NetworkManager manager, ulong clientId) =>
            manager != null && manager.ConnectedClients.TryGetValue(clientId, out var client) ? client.PlayerObject : null;

        /// <summary>
        /// True when this player has a skeleton body registered with a spawned, authoritative world. Only then can the
        /// disassembly obstacle and the death-based wipe detection read real state.
        /// </summary>
        public static bool TrySkeleton(NetworkObject player, out SkeletonBody body, out SkeletonWorld world)
        {
            body = null; world = null;
            if (player == null) return false;
            body = player.GetComponent<SkeletonBody>();
            world = World;
            if (body == null || world == null || !world.IsSpawned || !world.Authority || !body.IsSpawned) return false;
            return world.Body(body.BodyId) == body;
        }

        /// <summary>Reads confirmed death. <paramref name="known"/> is false when the body has no skeleton system.</summary>
        public static bool IsAshDead(NetworkObject player, out bool known)
        {
            known = TrySkeleton(player, out var body, out _);
            return known && body.AshDead;
        }

        public static bool IsSkullInstalled(NetworkObject player)
        {
            return TrySkeleton(player, out var body, out var world) && world.Installed(body.BodyId, SkeletonSlot.Skull) != null;
        }
    }
}
