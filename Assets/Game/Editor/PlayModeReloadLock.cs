using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Locks assembly reloads for as long as the editor is in play mode.
    ///
    /// An in-play domain reload half-kills MonoBehaviours: Unity stops calling their
    /// Update/LateUpdate, interface-typed and delegate fields come back null, and every character
    /// glides frozen in its last pose — four play tests have ended that way. The editor pref
    /// <c>ScriptCompilationDuringPlay = 1</c> (Recompile After Finished Playing) queues ORDINARY
    /// compiles, but it does not stop a FORCED synchronous recompile — and the MCP bridge this
    /// project is driven through issues exactly those on its refresh calls, from any of the agent
    /// sessions that share the editor. The log line to look for is "Reloading assemblies after
    /// forced synchronous recompile", four of which sat right before the last frozen play test.
    ///
    /// <see cref="EditorApplication.LockReloadAssemblies"/> is the hard guarantee underneath both:
    /// compilation may run whenever it likes, the RELOAD waits until the lock lifts. Locked on
    /// entering play, unlocked on returning to edit mode — where the queued reload then lands
    /// immediately and harmlessly.
    ///
    /// The lock/unlock pair is refcounted by Unity, so the one thing this class must never do is
    /// unlock without having locked, or lock twice for one play session — hence the flag, and
    /// hence re-asserting it from the static constructor after the domain reloads that DO happen
    /// (entering play with domain reload enabled would be one; a reload queued from play landing
    /// at exit is another — the constructor runs again and the flag starts false, matching the
    /// fresh domain's lock count of zero).
    /// </summary>
    [InitializeOnLoad]
    public static class PlayModeReloadLock
    {
        private static bool holdingLock;

        static PlayModeReloadLock()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;

            // The domain can be born INSIDE play mode (fast play mode off, or a reload that
            // slipped through before this class existed). A fresh domain holds no lock, so take
            // it now or the whole session runs unprotected.
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                TakeLock();
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            switch (change)
            {
                case PlayModeStateChange.ExitingEditMode:
                    TakeLock();
                    break;
                case PlayModeStateChange.EnteredEditMode:
                    ReleaseLock();
                    break;
            }
        }

        private static void TakeLock()
        {
            if (holdingLock)
            {
                return;
            }

            EditorApplication.LockReloadAssemblies();
            holdingLock = true;
        }

        private static void ReleaseLock()
        {
            if (!holdingLock)
            {
                return;
            }

            EditorApplication.UnlockReloadAssemblies();
            holdingLock = false;
            Debug.Log("[DarkFantasy] Play ended; assembly reloads unlocked — queued compiles land now.");
        }
    }
}
