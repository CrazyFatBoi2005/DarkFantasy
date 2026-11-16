using System.Collections.Generic;
using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.Cadence
{
    /// <summary>
    /// Runs the 8 fps rule for every character without anyone having to remember it.
    ///
    /// At the very start of each frame it restores held poses before any script reads the bones (this covers frames
    /// that render nothing, where the after-render restore of <see cref="PoseCadenceHold"/> never runs). Twice a
    /// second it also finds characters that have no pose hold yet — anything with an Animator or the procedural rig
    /// over skinned bones, in any scene, including ones spawned later over the network — and gives them one. A new
    /// NPC or a new scene therefore shows 8 fps poses with no setup.
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    public sealed class PoseCadenceFrameStart : MonoBehaviour
    {
        private const float ScanSeconds = .5f;
        private float nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var go = new GameObject(nameof(PoseCadenceFrameStart)) { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<PoseCadenceFrameStart>();
            InstallOnCharacters();
        }

        private void Update()
        {
            PoseCadenceHold.RestoreAll();
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + ScanSeconds;
            InstallOnCharacters();
        }

        /// <summary>Adds a pose hold to every loaded character that lacks one. Returns how many were added.</summary>
        public static int InstallOnCharacters()
        {
            int added = 0;
            var roots = new List<GameObject>();
            foreach (var a in Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                roots.Add(a.gameObject);
            foreach (var r in Object.FindObjectsByType<ProceduralRig>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                roots.Add(r.gameObject);
            foreach (var root in roots)
                if (NeedsHold(root)) { root.AddComponent<PoseCadenceHold>(); added++; }
            return added;
        }

        /// <summary>
        /// A character root needs a hold when it animates skinned bones and neither it nor a parent has a hold yet.
        /// UI animators (no skinned mesh) and characters already covered by a parent's hold are skipped.
        /// </summary>
        public static bool NeedsHold(GameObject root)
        {
            if (root == null || root.GetComponentInParent<PoseCadenceHold>(true) != null) return false;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.bones != null && smr.bones.Length > 1) return true;
            return false;
        }
    }
}
