using UnityEngine;

namespace DarkFantasy.Net
{
    /// <summary>
    /// The build identity rooms are filtered by, so a player never sees a room from a build their
    /// copy cannot talk to. Application.version alone does not change between team builds, so the
    /// Git commit is appended: a player build reads the stamp the build step writes into Resources,
    /// and the editor gets it from the checkout (see the editor-only SessionVersionStamp).
    /// Editor and player built from the same commit therefore see each other's rooms.
    /// </summary>
    public static class SessionVersion
    {
        public const string StampResource = "SessionBuildStamp";

        /// <summary>Set by the editor from the checkout's HEAD; empty in player builds.</summary>
        public static string EditorCommit { get; set; } = "";

        static string cached;

        public static string Current
        {
            get
            {
                if (cached != null) return cached;
                string commit = EditorCommit;
                if (string.IsNullOrEmpty(commit))
                {
                    var stamp = Resources.Load<TextAsset>(StampResource);
                    commit = stamp != null ? stamp.text.Trim() : "";
                }
                cached = Compose(Application.version, commit);
                return cached;
            }
        }

        /// <summary>"2.1.1+abc1234", or just the version when no commit is known.</summary>
        public static string Compose(string version, string commit)
        {
            version = string.IsNullOrWhiteSpace(version) ? "0" : version.Trim();
            commit = string.IsNullOrWhiteSpace(commit) ? "" : commit.Trim();
            if (commit.Length > 12) commit = commit.Substring(0, 12);
            string value = commit.Length == 0 ? version : version + "+" + commit;
            // Indexed lobby properties are capped at 128 bytes.
            return value.Length <= 120 ? value : value.Substring(0, 120);
        }

        public static void ResetCache() => cached = null;
    }
}
