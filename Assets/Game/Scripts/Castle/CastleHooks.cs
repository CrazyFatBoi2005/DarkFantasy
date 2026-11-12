using Unity.Netcode;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Static entry points other systems call. Departure hooks are invoked from <c>PortalSessionFlow</c>, the checkpoint
    /// hooks from a level's own checkpoint system, the failure and success reports from whatever decides that the
    /// sortie ended. Every call is server-only, idempotent and a no-op without a running server or a sortie.
    /// </summary>
    public static class CastleHooks
    {
        /// <summary>Server. False while the tutorial is present and some player still has no item. Always true without a tutorial.</summary>
        public static bool DepartureAllowed(NetworkManager manager)
        {
            if (manager == null || !manager.IsServer) return true;
            var runtime = CastleSessionRuntime.Find(manager);
            return runtime == null || runtime.DepartureAllowed();
        }

        /// <summary>Server. The departure is the first checkpoint; call once the expedition load has actually started.</summary>
        public static void Departed(NetworkManager manager)
        {
            if (manager == null || !manager.IsServer) return;
            CastleSessionRuntime.For(manager).ServerBeginDeparture();
        }

        /// <summary>
        /// Server. A level saved a checkpoint of its own (<paramref name="id"/> is stable and unique per level). The castle
        /// captures currency, owned and equipped items and ownership at this moment. Repeating an id does nothing.
        /// </summary>
        public static bool CheckpointSaved(string id)
        {
            var runtime = ServerRuntime();
            return runtime != null && runtime.ServerSaveCheckpoint(id);
        }

        /// <summary>
        /// Server. The level restored its world to its last checkpoint after a wipe. The castle restores the economy to the
        /// same moment and counts the fall and the return. A duplicate signal for the same restore does nothing.
        /// </summary>
        public static bool CheckpointRestored()
        {
            var runtime = ServerRuntime();
            return runtime != null && runtime.ServerCheckpointRestored();
        }

        /// <summary>
        /// Server. Whole team is out in a level that has no restore of its own: the economy returns to the last checkpoint
        /// (the departure unless the level saved more) and the team goes back to the hub. Idempotent.
        /// </summary>
        public static bool ReportTeamDown()
        {
            var runtime = ServerRuntime();
            return runtime != null && runtime.ServerReportTeamDown();
        }

        /// <summary>Server. The sortie ended well: loot is committed, later failure signals are ignored, the team returns to the hub.</summary>
        public static bool ReportSortieSucceeded()
        {
            var runtime = ServerRuntime();
            return runtime != null && runtime.ServerReportSortieSucceeded();
        }

        /// <summary>Server. Level-side currency award once per key per player per checkpoint segment; it vanishes with a restore to the checkpoint it followed.</summary>
        public static bool AwardCurrency(ulong clientId, string key, int amount)
        {
            var runtime = ServerRuntime();
            return runtime != null && runtime.ServerAward(clientId, key, amount);
        }

        private static CastleSessionRuntime ServerRuntime()
        {
            var manager = NetworkManager.Singleton;
            return manager == null || !manager.IsListening || !manager.IsServer ? null : CastleSessionRuntime.Find(manager);
        }
    }
}
