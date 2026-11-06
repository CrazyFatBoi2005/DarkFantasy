using System.Globalization;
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
            var text = new StringBuilder();
            string path = AssetDatabase.GetAssetPath(model);
            if (!string.IsNullOrEmpty(path))
                text.Append(AssetDatabase.GetAssetDependencyHash(path));
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                text.Append(AnimationUtility.CalculateTransformPath(t, model.transform)).Append('|');
                foreach (var f in new[] { t.localPosition.x, t.localPosition.y, t.localPosition.z, t.localRotation.x, t.localRotation.y, t.localRotation.z, t.localRotation.w, t.localScale.x, t.localScale.y, t.localScale.z })
                    text.Append(f.ToString("R", CultureInfo.InvariantCulture)).Append(',');
            }
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (skin.sharedMesh != null)
                    foreach (var matrix in skin.sharedMesh.bindposes)
                        for (int i = 0; i < 16; i++)
                            text.Append(matrix[i].ToString("R", CultureInfo.InvariantCulture)).Append(',');
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString())).Select(b => b.ToString("x2")));
        }
    }
}
