using System.Collections.Generic;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Turns "every connected player is dead" into one stable signal. The state has to hold for a grace time, so a
    /// level that revives the team in the same moment (its own checkpoint restore) never triggers a second restore.
    /// After it fires, the tracker waits until somebody is alive again before it can fire a second time.
    /// </summary>
    public sealed class TeamWipeTracker
    {
        private double deadSince = double.NaN;
        private bool fired;

        public double GraceSeconds { get; }
        public TeamWipeTracker(double graceSeconds) { GraceSeconds = graceSeconds < 0 ? 0 : graceSeconds; }

        public void Reset() { deadSince = double.NaN; fired = false; }

        /// <summary>
        /// Feed the current state every tick. <paramref name="knownCount"/> is how many players were readable (a player
        /// without a skeleton system counts as unknown and keeps the team "not wiped"); <paramref name="deadCount"/> how
        /// many of the connected players are dead. Returns true exactly once per wipe.
        /// </summary>
        public bool Tick(double now, int connectedCount, int knownCount, int deadCount)
        {
            bool allDead = connectedCount > 0 && knownCount == connectedCount && deadCount == connectedCount;
            if (!allDead) { deadSince = double.NaN; fired = false; return false; }
            if (double.IsNaN(deadSince)) deadSince = now;
            if (fired || now - deadSince < GraceSeconds) return false;
            fired = true;
            return true;
        }
    }
}
