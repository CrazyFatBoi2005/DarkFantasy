using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace UHPA.Editor.Analysis
{
    public static class RigFingerprint
    {
        public static string Compute(GameObject model)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));
            var text = new StringBuilder("UHPA source fingerprint v2\n");
            string path = AssetDatabase.GetAssetPath(model);
            if (!string.IsNullOrEmpty(path))
            {
                // Dependency hashes identify imported artifacts, including target platform and
                // importer version. A saved profile must instead identify portable source inputs.
                foreach (string dependency in AssetDatabase.GetDependencies(path, true)
                    .Append(path).Distinct(StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal))
                {
                    string relative = dependency.Replace('\\', '/');
                    if (!relative.StartsWith("Assets/", StringComparison.Ordinal) &&
                        !relative.StartsWith("Packages/", StringComparison.Ordinal))
                        continue;
                    Append(text, relative);
                    AppendSource(text, relative);
                    AppendSource(text, relative + ".meta");
                }
            }
            else
            {
                // Synthetic, unsaved rigs have no source files. Sort by semantic path so
                // sibling traversal order cannot change their fingerprint.
                var root = model.transform;
                foreach (var t in model.GetComponentsInChildren<Transform>(true)
                    .OrderBy(t => AnimationUtility.CalculateTransformPath(t, root), StringComparer.Ordinal))
                {
                    Append(text, AnimationUtility.CalculateTransformPath(t, root));
                    foreach (float value in new[] { t.localPosition.x, t.localPosition.y, t.localPosition.z,
                        t.localRotation.x, t.localRotation.y, t.localRotation.z, t.localRotation.w,
                        t.localScale.x, t.localScale.y, t.localScale.z })
                        Append(text, value.ToString("R", CultureInfo.InvariantCulture));
                }
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .OrderBy(skin => AnimationUtility.CalculateTransformPath(skin.transform, root), StringComparer.Ordinal))
                {
                    Append(text, AnimationUtility.CalculateTransformPath(skin.transform, root));
                    foreach (var bone in skin.bones)
                        Append(text, bone == null ? "<missing>" : AnimationUtility.CalculateTransformPath(bone, root));
                    if (skin.sharedMesh == null)
                        continue;
                    foreach (var matrix in skin.sharedMesh.bindposes)
                        for (int i = 0; i < 16; i++)
                            Append(text, matrix[i].ToString("R", CultureInfo.InvariantCulture));
                }
            }
            using (var sha = SHA256.Create())
                return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString())));
        }

        private static void AppendSource(StringBuilder text, string projectRelativePath)
        {
            // Package assets can reside in the package cache; the resolved absolute path
            // is used only to open a file, never as fingerprint input.
            string filePath = projectRelativePath;
            if (projectRelativePath.StartsWith("Packages/", StringComparison.Ordinal))
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(projectRelativePath);
                if (package != null)
                    filePath = Path.Combine(package.resolvedPath, projectRelativePath.Substring(package.assetPath.Length).TrimStart('/'));
            }
            if (!File.Exists(filePath))
            {
                Append(text, "<no-source-file>");
                return;
            }
            using (var sha = SHA256.Create())
            {
                string extension = Path.GetExtension(filePath).ToLowerInvariant();
                if (extension == ".meta" || extension == ".prefab" || extension == ".asset" || extension == ".mat" ||
                    extension == ".unity" || extension == ".anim" || extension == ".controller" || extension == ".json")
                {
                    // Git may check textual Unity files out with CRLF on another machine.
                    byte[] bytes = File.ReadAllBytes(filePath);
                    if (Array.IndexOf(bytes, (byte)0) >= 0)
                        Append(text, Hex(sha.ComputeHash(bytes)));
                    else
                    {
                        string content = Encoding.UTF8.GetString(bytes).Replace("\r\n", "\n").Replace('\r', '\n');
                        Append(text, Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(content))));
                    }
                }
                else
                {
                    using (var stream = File.OpenRead(filePath))
                        Append(text, Hex(sha.ComputeHash(stream)));
                }
            }
        }

        private static void Append(StringBuilder text, string value) => text.Append(value.Length).Append(':').Append(value);
        private static string Hex(byte[] hash) => string.Concat(hash.Select(value => value.ToString("x2", CultureInfo.InvariantCulture)));
    }
}
