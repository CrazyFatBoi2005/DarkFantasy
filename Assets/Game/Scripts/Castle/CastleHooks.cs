using Unity.Netcode;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Static entry points other systems call. Departure hooks are invoked from <c>PortalSessionFlow</c>;
    /// failure reports come from whatever decides that the team lost (no death system exists yet).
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

        /// <summary>Server. Captures the team checkpoint; call once the expedition load has actually started.</summary>
        public static void Departed(NetworkManager manager)
        {
            if (manager == null || !manager.IsServer) return;
            CastleSessionRuntime.For(manager).ServerBeginDeparture();
        }

        /// <summary>Server. Whole team is out: full rollback to the last departure and return to the hub. Idempotent per attempt.</summary>
        public static bool ReportTeamDown()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer) return false;
            var runtime = CastleSessionRuntime.Find(manager);
            return runtime != null && runtime.ServerReportTeamDown();
        }

        /// <summary>Server. The sortie ended well: later failure signals for it are ignored.</summary>
        public static bool ReportSortieSucceeded()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer) return false;
            var runtime = CastleSessionRuntime.Find(manager);
            return runtime != null && runtime.ServerReportSortieSucceeded();
        }
    }
}
