using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    // Explicit preview only: no initialization hook, runtime component, asset import changes or automatic save.
    public static class PresentationGardenVisualPass
    {
        public const string ModelPath = "Assets/AssetReview/food-kit/FBX_Models/cabbage.fbx";
        public const string VisualName = "Presentation | leafy cabbage";
        const string Label = "Preview existing leafy garden crop";

        [MenuItem("Dark Fantasy/Franks Conveyor/Preview Garden Crop Silhouettes")]
        public static void Preview()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Saved clean FranksConveyor in Edit mode required. Diagnostic confirmation precedes this preview.");
            var farm = scene.GetRootGameObjects().Single(g => g.name == "04 | Spacious surface farm");
            var crops = farm.transform.Cast<Transform>().Where(t => t.name == "Cabbage" && t.gameObject.activeInHierarchy)
                .OrderBy(t => t.position.x).ThenBy(t => t.position.z).ToArray();
            if (crops.Length != 48) throw new InvalidOperationException("Expected the audited four rows of twelve crops.");
            if (crops.All(t => t.Find(VisualName))) return;
            if (crops.Any(t => t.Find(VisualName))) throw new InvalidOperationException("Partial crop preview exists; Undo it before retry.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (!prefab || prefab.GetComponentsInChildren<MeshRenderer>(true).Length == 0 || prefab.GetComponentsInChildren<Collider>(true).Length != 0)
                throw new InvalidOperationException("Existing cabbage model must have mesh renderers and no colliders.");
            var terrain = scene.GetRootGameObjects().Single(g => g.name == TerrainRemodelPass.RootName).transform
                .Find("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();
            var gardenRoot = scene.GetRootGameObjects().Single(g => g.name == BackyardRebuildR3Pass.RootName).transform
                .Find("04 | Garden soil follows the lower shelf");
            if (!gardenRoot) throw new InvalidOperationException("Expected exact owned garden bed group.");
            var bedNames = Enumerable.Range(0, 4).Select(i => "CultivatedBed_" + i).ToArray();
            var bedObjects = gardenRoot.Cast<Transform>().Where(t => bedNames.Contains(t.name)).ToArray();
            if (bedObjects.Length != 4 || bedNames.Any(n => bedObjects.Count(t => t.name == n) != 1))
                throw new InvalidOperationException("Expected exactly CultivatedBed_0 through CultivatedBed_3 under the owned bed group.");
            var beds = bedObjects.Select(t => t.GetComponent<MeshCollider>()).ToArray();
            if (!terrain || !terrain.enabled || beds.Any(c => !c || !c.enabled || !c.gameObject.activeInHierarchy || !c.sharedMesh))
                throw new InvalidOperationException("Expected current terrain and four active enabled supported garden beds.");
            var supports = beds.Concat(new[] { terrain }).Where(c => c.enabled).ToArray();
            var oldRenderers = crops.Select(t => t.GetComponent<MeshRenderer>()).ToArray();
            if (oldRenderers.Any(r => !r || !r.enabled || !r.sharedMaterial)) throw new InvalidOperationException("Expected enabled original crop visual/material.");
            var matrices = crops.Select(t => t.localToWorldMatrix).ToArray();
            // Only support colliders are queried; other props and the original crop colliders cannot catch grounding rays.
            float Support(Vector3 p)
            {
                float y = float.NegativeInfinity;
                foreach (var support in supports)
                    if (support.Raycast(new Ray(p + Vector3.up * 30, Vector3.down), out var hit, 60)) y = Mathf.Max(y, hit.point.y);
                if (float.IsNegativeInfinity(y)) throw new InvalidOperationException("Missing crop support at " + p);
                return y;
            }
            var ground = crops.Select(t => Support(t.position)).ToArray(); // Validate all positions before edits.
            Directory.CreateDirectory("output/garden-visual");
            File.Copy(scene.path, "output/garden-visual/Before_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".unity", false);
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName(Label);
            try
            {
                int totalTriangles = 0;
                for (int i = 0; i < crops.Length; i++)
                {
                    var crop = crops[i];
                    var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, crop);
                    visual.name = VisualName; visual.layer = crop.gameObject.layer;
                    Undo.RegisterCreatedObjectUndo(visual, Label);
                    // Preserve imported model orientation and scale; normalize actual world bounds, not FBX root assumptions.
                    visual.transform.Rotate(Vector3.up, (i * 137.508f) % 360, Space.World);
                    var renderers = visual.GetComponentsInChildren<MeshRenderer>(true);
                    foreach (var r in renderers) r.sharedMaterials = Enumerable.Repeat(oldRenderers[i].sharedMaterial, r.sharedMaterials.Length).ToArray();
                    Bounds Bounds() { var b = renderers[0].bounds; foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds); return b; }
                    var bounds = Bounds();
                    float size = .76f + ((i * 17) % 9) * .025f; // .76.. .96m; original collider and row placement stay untouched.
                    if (Mathf.Max(bounds.size.x, bounds.size.z) < .0001f) throw new InvalidOperationException("Empty cabbage bounds.");
                    visual.transform.localScale *= size / Mathf.Max(bounds.size.x, bounds.size.z);
                    var scale = visual.transform.localScale; scale.y *= .90f + ((i * 7) % 5) * .045f; visual.transform.localScale = scale;
                    bounds = Bounds(); var center = crop.position;
                    // Match the authored row centre; no lateral root/interaction/collider movement.
                    visual.transform.position += new Vector3(center.x - bounds.center.x, 0, center.z - bounds.center.z);
                    bounds = Bounds(); float supportY = ground[i];
                    foreach (var delta in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                        supportY = Mathf.Max(supportY, Support(center + delta * size * .22f));
                    visual.transform.position += Vector3.up * (supportY + .008f - bounds.min.y);
                    Undo.RecordObject(oldRenderers[i], Label); oldRenderers[i].enabled = false;
                    foreach (var f in visual.GetComponentsInChildren<MeshFilter>())
                        if (f.sharedMesh) for (int m = 0; m < f.sharedMesh.subMeshCount; m++) totalTriangles += (int)f.sharedMesh.GetIndexCount(m) / 3;
                    if (!crop.localToWorldMatrix.Equals(matrices[i])) throw new InvalidOperationException("Original crop pose changed.");
                }
                EditorSceneManager.MarkSceneDirty(scene); Undo.CollapseUndoOperations(group);
                string report = DateTime.UtcNow.ToString("O") + " Preview only; scene NOT saved. 48 imported cabbage visuals, existing green material reused.\nOriginal crop roots, row coordinates, interactions and colliders unchanged. Grounded against terrain and cultivated beds only.\nModel=" + ModelPath + "; total visible crop triangles=" + totalTriangles + ". Native visual/route review required before save.";
                File.WriteAllText("output/garden-visual/report.txt", report); Debug.Log("[DarkFantasy] " + report);
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }
    }
}
