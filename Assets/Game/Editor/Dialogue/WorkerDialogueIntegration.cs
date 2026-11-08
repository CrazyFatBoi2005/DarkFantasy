using System;
using System.IO;
using System.Linq;
using DarkFantasy.Dialogue;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class WorkerDialogueIntegration
    {
        public const string Output = "output/worker-dialogue";
        static WorkerDialogueIntegration() { EditorApplication.update += Poll; }
        private static void Poll()
        {
            if (!File.Exists(Output + "/install.request") || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Output + "/install.request");
            try { InstallBarn(); File.WriteAllText(Output + "/install-result.txt", "Installed and saved local worker dialogue. See scene and Console; runtime not verified."); }
            catch (Exception e) { Directory.CreateDirectory(Output); File.WriteAllText(Output + "/install-error.txt", e.ToString()); Debug.LogException(e); }
        }
        public static void InstallBarn()
        {
            Directory.CreateDirectory(Output);
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first");
            var scene = SceneManager.GetActiveScene();
            if (scene.name != "FranksConveyor" || scene.isDirty || string.IsNullOrEmpty(scene.path)) throw new InvalidOperationException("Requires saved clean active FranksConveyor");
            var barn = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "06 | Workers barn below");
            if (barn == null) throw new InvalidOperationException("Actual barn root missing");
            var floor = barn.GetComponentsInChildren<Collider>(true).FirstOrDefault(c => c.name == "Workers room floor");
            if (floor == null) throw new InvalidOperationException("Actual barn floor collider missing");
            Physics.SyncTransforms();
            var bounds = floor.bounds; Vector3 found = default; bool valid = false;
            // West wall is opposite the access bridge; bounds include the existing landscape relocation.
            foreach (float inset in new[] { 1.1f, 1.7f, 2.3f })
            {
                foreach (float t in new[] { .5f,.35f,.65f,.2f,.8f })
                {
                    var preferred = new Vector3(bounds.min.x + inset,bounds.max.y,Mathf.Lerp(bounds.min.z,bounds.max.z,t));
                    if (WorkerDialogueInstaller.TryPlacementOnSurface(floor,preferred,out found)) { valid=true;break; }
                }
                if(valid)break;
            }
            if (!valid) throw new InvalidOperationException("No free west-wall position in actual barn floor; installation refused");
            var backup = "Assets/Game/Scenes/Backups/FranksConveyor_before_worker_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
            if (!AssetDatabase.IsValidFolder("Assets/Game/Scenes/Backups")) AssetDatabase.CreateFolder("Assets/Game/Scenes","Backups");
            if (!AssetDatabase.CopyAsset(scene.path,backup)) throw new InvalidOperationException("Scene backup failed");
            WorkerDialogueInstaller.Install(found,Quaternion.Euler(0,-90,0));
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Scene save failed; backup: " + backup);
            File.WriteAllText(Output + "/placement.txt", "Floor bounds: " + bounds + "\nNPC: " + found + "\nBackup: " + backup);
        }
    }
}
