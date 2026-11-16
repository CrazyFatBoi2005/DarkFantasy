using UnityEngine;

namespace DarkFantasy.UI
{
    /// <summary>
    /// "The cursor is captured by the game", the condition every first-person action waits for. One place for it, so an automated
    /// playthrough (batch mode cannot capture the OS cursor) can say the cursor is captured without touching each system.
    /// </summary>
    public static class GameplayCursor
    {
        /// <summary>Set only by automated playthroughs. Never set by game code.</summary>
        public static bool SimulateLocked { get; set; }

        public static bool Locked => SimulateLocked || Cursor.lockState == CursorLockMode.Locked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => SimulateLocked = false;
    }
}
