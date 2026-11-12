using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>Local east coastline cut; main road and forest shortcut stay on retained land.</summary>
    public static class ForestCliffReveal
    {
        public const string RootName = "Forest cliff | scoped coastline";
        const string Art = "Assets/Game/Art/ForestCliffReveal";
        public static float EdgeX(float z)
        {
            if (z <= -67 || z >= -40) return 39;
            float fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-67, -61, z)) *
                         (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-46, -40, z)));
            float[] zs = { -89.36f, -80, -66, -52, -42, -34 };
            float[] xs = { 0, -4, 2, 9, 1, -5.64f };
            float centre = 0;
            for (int i = 0; i < zs.Length - 1; i++) if (z <= zs[i + 1])
            { float t = Mathf.InverseLerp(zs[i], zs[i + 1], z); centre = Mathf.Lerp(xs[i], xs[i + 1], t * t * (3 - 2 * t)); break; }
            return Mathf.Lerp(39, centre + 6, fade);
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Apply Forest Cliff Reveal")]
        public static void Apply()
        {
            FenceSceneMigration.RequireLegacyScene();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Cliff reveal requires saved idle FranksConveyor.");
            var roots = scene.GetRootGameObjects();
            var landscape = roots.Single(g => g.name == "01 | Cliff and forest approach");
            var plateau = landscape.transform.Cast<Transform>().Single(t => t.name == "Forest plateau");
            var bounds = plateau.GetComponent<Renderer>().bounds;
            if (Mathf.Abs(bounds.max.x - 39) > .1f || Mathf.Abs(bounds.min.x + 47) > .1f || Mathf.Abs(bounds.max.y) > .1f)
                throw new InvalidOperationException("Original plateau contract changed.");
            var soil = plateau.GetComponent<Renderer>().sharedMaterial;
            var river = landscape.transform.Cast<Transform>().Single(t => t.name == "Distant river").GetComponent<Renderer>().sharedMaterial;
            var stone = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksFarmArchitecture/Weathered_limestone.mat");
            var wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksFarmArchitecture/Old_oak.mat");
            if (stone == null || wood == null) throw new InvalidOperationException("Missing coastline materials.");
            Folder(Art); Folder(Art + "/Backups");
            string backup = AssetDatabase.GenerateUniqueAssetPath(Art + "/Backups/Before_coastline.unity");
            if (!EditorSceneManager.SaveScene(scene, backup, true)) throw new IOException("Backup failed.");
            string run = Art + "/Pass_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff"); Folder(run);
            Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup();
            try
            {
                var previous = roots.SingleOrDefault(g => g.name == RootName);
                var go = new GameObject(RootName + " (building)"); Undo.RegisterCreatedObjectUndo(go, "Cliff coastline");
                var top = new List<Vector3>(); var wall = new List<Vector3>(); var water = new List<Vector3>(); var triangles = new List<int>();
                const int rows = 221;
                for (int i = 0; i < rows; i++)
                {
                    float z = -110 + i * .5f, edge = EdgeX(z);
                    top.Add(new Vector3(-47, 0, z)); top.Add(new Vector3(edge, 0, z));
                    wall.Add(new Vector3(edge, 0, z)); wall.Add(new Vector3(edge + .4f, -30, z));
                    water.Add(new Vector3(edge + .4f, -29.85f, z)); water.Add(new Vector3(40, -29.85f, z));
                    if (i == rows - 1) continue;
                    int a = i * 2; triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                }
                MeshPart(go.transform, run, "Retained plateau floor", top, triangles, soil, true);
                MeshPart(go.transform, run, "Exposed cliff face", wall, triangles, stone, true);
                MeshPart(go.transform, run, "River at cliff foot", water, triangles, river, false);
                for (float z = -67; z < -40; z += 1.5f)
                {
                    Vector3 a = new Vector3(EdgeX(z) - .55f, .9f, z), b = new Vector3(EdgeX(Mathf.Min(z + 1.5f, -40)) - .55f, .9f, Mathf.Min(z + 1.5f, -40));
                    Beam(go.transform, "Cliff guard rail", a, b, .16f, wood);
                    Beam(go.transform, "Cliff lower rail", a - Vector3.up * .5f, b - Vector3.up * .5f, .13f, wood);
                    Beam(go.transform, "Cliff guard post", new Vector3(a.x, 0, a.z), new Vector3(a.x, 1.15f, a.z), .22f, wood);
                    // Invisible continuous guard matches the visibly fenced edge, preventing gaps between rails.
                    var guard = new GameObject("Guard collision"); guard.transform.SetParent(go.transform); guard.transform.position = (a + b) * .5f - Vector3.up * .3f;
                    guard.transform.rotation = Quaternion.LookRotation(b - a); guard.AddComponent<BoxCollider>().size = new Vector3(.24f, 1.25f, Vector3.Distance(a, b) + .15f);
                }
                var disabled = new List<string>();
                // Only direct visual scenery beyond the cut; never interactables or nested authored roots.
                foreach (var root in roots.Where(r => r.name == "01 | Cliff and forest approach" || r.name == "14 | Worn earth vegetation and wind"))
                    foreach (Transform t in root.transform)
                    {
                        if (t == plateau || !t.gameObject.activeSelf) continue;
                        var rr = t.GetComponentsInChildren<Renderer>(); if (rr.Length == 0) continue;
                        if (!(t.name.StartsWith("Pine") || t.name.StartsWith("Rock") || t.name.StartsWith("Grass") || t.name.StartsWith("Bush") || t.name == "Natural cliff buttress")) continue;
                        Bounds b = rr[0].bounds; foreach (var r in rr) b.Encapsulate(r.bounds);
                        if (b.center.z <= -67 || b.center.z >= -40 || b.center.x <= EdgeX(b.center.z) - .5f) continue;
                        Undo.RecordObject(t.gameObject, "Disable unsupported local scenery"); t.gameObject.SetActive(false); disabled.Add(t.name + " " + b.center);
                    }
                Undo.RecordObject(plateau.gameObject, "Retain original plateau disabled"); plateau.gameObject.SetActive(false);
                if (previous != null) Undo.DestroyObjectImmediate(previous); go.name = RootName;
                AssetDatabase.SaveAssets(); Physics.SyncTransforms(); EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Scene save failed.");
                File.WriteAllText(run + "/handoff.txt", "Apply ForestApproachPass next before Play. Original plateau retained disabled. Backup " + backup + "\nDisabled: " + string.Join("\n", disabled) + "\nValidate both routes, visible/collision edge, player-eye main-road drop reveal. No PASS claimed.");
                Undo.CollapseUndoOperations(undo); Debug.Log("[DarkFantasy] Cliff coastline saved; reapply ForestApproachPass before Play.");
            }
            catch { Undo.RevertAllDownToGroup(undo); throw; }
        }
        public static string ValidateEdge()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath) return "CLIFF UNVERIFIED: wrong scene";
            var lines = new List<string>();
            foreach (float z in new[] { -60f, -56f, -52f, -48f })
            {
                float edge = EdgeX(z);
                var inside = Physics.RaycastAll(new Vector3(edge - 1.25f, 3, z), Vector3.down, 6, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => h.collider.gameObject.scene == scene && h.normal.y > .8f && h.point.y < .4f).ToArray();
                var outside = Physics.RaycastAll(new Vector3(edge + .8f, 3, z), Vector3.down, 6, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => h.collider.gameObject.scene == scene && h.normal.y > .8f).ToArray();
                lines.Add("z=" + z + " east=" + edge.ToString("F2") + " retained-floor=" + (inside.Length > 0) + " unsupported-top-colliders=" + outside.Length);
            }
            return string.Join("\n", lines) + "\nStatic rays only; runtime guard, both route traversal, and main-road eye-level drop visibility require Play evidence.";
        }

        static void MeshPart(Transform root, string run, string name, List<Vector3> vertices, List<int> indices, Material material, bool collision)
        {
            var mesh = new Mesh { name = name }; mesh.SetVertices(vertices); mesh.SetTriangles(indices, 0);
            mesh.SetUVs(0, vertices.Select(p => new Vector2(p.z * .2f, (name.Contains("face") ? p.y : p.x) * .2f)).ToList()); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, run + "/" + name.Replace(' ', '_') + ".asset");
            var go = new GameObject(name); go.transform.SetParent(root); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (collision) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
        static void Beam(Transform root, string name, Vector3 a, Vector3 b, float width, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(root); go.transform.position = (a + b) / 2;
            go.transform.localScale = new Vector3(width, Vector3.Distance(a, b), width); go.transform.rotation = Quaternion.FromToRotation(Vector3.up, b - a);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>()); go.GetComponent<Renderer>().sharedMaterial = mat;
        }
        static void Folder(string path) { if (AssetDatabase.IsValidFolder(path)) return; string p = Path.GetDirectoryName(path).Replace('\\', '/'); Folder(p); AssetDatabase.CreateFolder(p, Path.GetFileName(path)); }
    }
}
