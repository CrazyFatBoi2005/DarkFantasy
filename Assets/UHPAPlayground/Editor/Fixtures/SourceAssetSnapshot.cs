using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
namespace UHPA.Playground.Editor
{
    [Serializable]
    public sealed class SourceAssetChange
    {
        public string Path
        {
            get;
        }
        public string Before
        {
            get;
        }
        public string After
        {
            get;
        }
        public SourceAssetChange(string path, string before, string after)
        {
            Path = path;
            Before = before;
            After = after;
        }
    }
    public sealed class SourceAssetSnapshot
    {
        private readonly Dictionary<string, string> hashes;
        public IReadOnlyDictionary<string, string> Hashes => hashes;
        private SourceAssetSnapshot(Dictionary<string, string> values)
        {
            hashes = values;
        }
        public static string HashFile(string path)
        {
            if (!File.Exists(path))
                return "missing";
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        public static string HashText(string value)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
        }
        public static SourceAssetSnapshot Capture(string assetPath)
        {
            var paths = AssetDatabase.GetDependencies(assetPath, true).Concat(new[] { assetPath }).Distinct().Where(p => p.StartsWith("Assets/", StringComparison.Ordinal)).ToArray();
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var path in paths)
            {
                result[path] = HashFile(path);
                result[path + ".meta"] = HashFile(path + ".meta");
            }
            return new SourceAssetSnapshot(result);
        }
        public SourceAssetChange[] Compare(SourceAssetSnapshot later)
        {
            return hashes.Keys.Union(later.hashes.Keys).OrderBy(p => p, StringComparer.Ordinal)
                .Select(p => new SourceAssetChange(p, hashes.TryGetValue(p, out var a) ? a : "missing", later.hashes.TryGetValue(p, out var b) ? b : "missing"))
                .Where(c => c.Before != c.After).ToArray();
        }
    }
}
