using System.Linq;
using DarkFantasy.Paths;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTests
{
    public static class WaypointPathPersistenceVerifier
    {
        public static void Verify()
        {
            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            var paths = roots.SelectMany(r=>r.GetComponentsInChildren<WaypointPath>()).Where(p=>p.isActiveAndEnabled).ToArray();
            Assert.IsNotEmpty(paths);
            foreach(var path in paths)
            {
                Assert.IsFalse(path.GeneratedMesh, path.name);
                Assert.IsFalse(path.TryGetComponent<MeshFilter>(out var mesh) && mesh.sharedMesh, path.name);
                Assert.IsTrue(path.GroundColliders.Any(c=>c && c.TryGetComponent<GroundPathMask>(out var mask)
                    && mask.Mask && AssetDatabase.Contains(mask.Mask)), path.name);
            }
        }
    }
}
