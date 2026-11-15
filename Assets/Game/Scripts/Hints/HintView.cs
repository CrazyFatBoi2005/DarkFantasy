using DarkFantasy.Net;
using UnityEngine;

namespace DarkFantasy.Hints
{
    /// <summary>Which camera and body belong to THIS machine's player. Cached; no scene search in Update.</summary>
    public static class HintView
    {
        private static Camera cached;
        private static float nextLookup;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { cached = null; nextLookup = 0f; }

        /// <summary>The camera of the local player, else the main camera. Re-resolved at most twice a second.</summary>
        public static Camera LocalCamera
        {
            get
            {
                if (cached != null && cached.isActiveAndEnabled) return cached;
                if (Time.unscaledTime < nextLookup) return cached;
                nextLookup = Time.unscaledTime + .5f;
                Camera found = null;
                var local = NetPlayer.Local;
                if (local != null) foreach (var c in local.GetComponentsInChildren<Camera>(false)) if (c.isActiveAndEnabled) { found = c; break; }
                if (found == null) found = Camera.main;
                cached = found;
                return cached;
            }
        }

        public static Vector3 LocalEyePosition
        {
            get
            {
                var cam = LocalCamera;
                if (cam != null) return cam.transform.position;
                var local = NetPlayer.Local;
                return local != null ? local.transform.position + Vector3.up * 1.6f : Vector3.zero;
            }
        }
    }
}
